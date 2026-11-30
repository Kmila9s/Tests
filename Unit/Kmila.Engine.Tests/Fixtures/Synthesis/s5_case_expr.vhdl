-- S5: a case on an expression, on a slice and with a constant choice is still a multiplexer.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity s5_case_expr is
  port (sel : in std_logic_vector(3 downto 0); a, b, c : in std_logic; y, z : out std_logic);
end entity;

architecture rtl of s5_case_expr is
  constant TWO : integer := 2;
begin
  process (sel, a, b, c)
  begin
    case to_integer(unsigned(sel)) is
      when 0 => y <= a;
      when TWO => y <= b;
      when others => y <= c;
    end case;
  end process;

  process (sel, a, b)
  begin
    case sel(1 downto 0) is
      when "01" => z <= a;
      when others => z <= b;
    end case;
  end process;
end architecture;
