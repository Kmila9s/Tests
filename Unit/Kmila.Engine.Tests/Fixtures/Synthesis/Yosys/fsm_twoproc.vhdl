-- v3.2.7 L5 (own design, MIT): a two-process detector of "110" with a synchronous reset; the next state is a signal of
-- its own (`nxt`) and its case has `when others`. yosys's fsm_detect follows the next state through that signal and
-- recodes the register one-hot (the reset multiplexer reads an input, so the circuit is not self-resetting).
library ieee; use ieee.std_logic_1164.all;
entity fsm_twoproc is port (clk, rst, x : in std_logic; hit : out std_logic); end;
architecture rtl of fsm_twoproc is
  type state_t is (S0, S1, S11, S110);
  signal cur, nxt : state_t;
begin
  process (clk) begin
    if rising_edge(clk) then
      if rst = '1' then cur <= S0; else cur <= nxt; end if;
    end if;
  end process;
  process (cur, x) begin
    case cur is
      when S0   => if x = '1' then nxt <= S1; else nxt <= S0; end if;
      when S1   => if x = '1' then nxt <= S11; else nxt <= S0; end if;
      when S11  => if x = '0' then nxt <= S110; else nxt <= S11; end if;
      when S110 => if x = '1' then nxt <= S1; else nxt <= S0; end if;
      when others => nxt <= S0;
    end case;
  end process;
  hit <= '1' when cur = S110 else '0';
end;
