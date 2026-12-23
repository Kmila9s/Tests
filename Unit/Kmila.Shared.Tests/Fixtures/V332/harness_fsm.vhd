-- v3.3.2 F: an FSM whose command input and state output are enumerations of a package.
library ieee;
use ieee.std_logic_1164.all;
use work.harness_types_pkg.all;
entity harness_fsm is
  port (clk, rst : in std_logic; cmd : in cmd_t; st : out state);
end entity;
architecture rtl of harness_fsm is
  signal s : state := idle;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        s <= idle;
      else
        case s is
          when idle => if cmd = go then s <= run; end if;
          when run  => s <= done;
          when done => if cmd = stop then s <= idle; end if;
        end case;
      end if;
    end if;
  end process;
  st <= s;
end architecture;
