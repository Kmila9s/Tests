-- v3.2.7 L5 (own design, MIT): the detector of fsm_twoproc with an asynchronous reset and `nxt <= cur` before a case that
-- names every state (as a control unit writes it). GHDL gives that case an 'X' default, so with no comparison true the
-- next state is a constant: fsm_detect finds it self-resetting and keeps the encoding.
library ieee; use ieee.std_logic_1164.all;
entity fsm_twoproc_full is port (clk, rst, x : in std_logic; hit : out std_logic); end;
architecture rtl of fsm_twoproc_full is
  type state_t is (S0, S1, S11, S110);
  signal cur, nxt : state_t;
begin
  process (clk, rst) begin
    if rst = '1' then cur <= S0;
    elsif rising_edge(clk) then cur <= nxt;
    end if;
  end process;
  process (cur, x) begin
    nxt <= cur;
    case cur is
      when S0   => if x = '1' then nxt <= S1; end if;
      when S1   => if x = '1' then nxt <= S11; else nxt <= S0; end if;
      when S11  => if x = '0' then nxt <= S110; end if;
      when S110 => if x = '1' then nxt <= S1; else nxt <= S0; end if;
    end case;
  end process;
  hit <= '1' when cur = S110 else '0';
end;
