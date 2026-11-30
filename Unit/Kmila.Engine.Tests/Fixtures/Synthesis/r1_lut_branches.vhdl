-- R1: the counter's adder lives in the elsif branch; LUTs must count every branch.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity r1_lut_branches is
  port (clk, rst : in std_logic; q : out std_logic_vector(7 downto 0));
end entity;

architecture rtl of r1_lut_branches is
  signal cnt : unsigned(7 downto 0) := (others => '0');
begin
  process (clk, rst)
  begin
    if rst = '1' then
      cnt <= (others => '0');
    elsif rising_edge(clk) then
      cnt <= cnt + 1;
    end if;
  end process;
  q <= std_logic_vector(cnt);
end architecture;
